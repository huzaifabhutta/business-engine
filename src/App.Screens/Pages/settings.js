// Devices, printers and PINs.

import * as api from "./api.js";
import { action, field, h, openSheet, say, show } from "./dom.js";
import { printerSettings } from "./printers.js";
import { shortCode } from "./start.js";
import { explain, t } from "./words.js";

const problem = error => say(explain(error), "bad");

export function devicesPage(site, printing) {
  return {
    name: "settings",
    title: "settings",
    roles: ["Manager", "Owner"],
    open(page) {
      const list = h("div", { class: "rows" });
      const printers = printerSettings(printing);
      show(page,
        h("section", {}, h("h1", {}, t("devices")), address(), list), printers.section,
        api.person().role === "Owner" && h("section", {}, h("h1", {}, t("staff")), h("div", { class: "rows" }, site.staff.map(person))));
      const update = async () => {
        const order = { Waiting: 0, Approved: 1, Blocked: 2 };
        const devices = (await api.ask("ListDevices")).sort((a, b) => order[a.state] - order[b.state] || a.name.localeCompare(b.name));
        show(list, devices.map(d => row(d, update)));
      };
      update().catch(problem);
      printers.update().catch(problem);
      const timer = setInterval(() => update().catch(() => {}), 5000);
      return {
        close: () => clearInterval(timer),
        // An open list would close when it is drawn again, so not with every order.
        update: async type => { if (type === null || type.startsWith("device.") || type === "restaurant.save-place") await printers.update(); },
      };
    },
  };
}

function address() {
  const others = api.addressForOthers();
  return h("p", { class: "hint" }, others ? [t("devices.connect"), " ", h("strong", { dir: "ltr" }, others)] : t("devices.only-here"));
}

function row(device, update) {
  const isThis = device.deviceId === api.device().deviceId;
  return h("div", { class: `row ${device.state.toLowerCase()}` },
    h("div", {}, h("strong", {}, device.name), h("span", { class: "code" }, shortCode(device.deviceId)),
      h("small", {}, isThis ? t("devices.this") : t(`devices.${device.state}`), device.stationCode && ` · ${t("devices.station")}: ${device.stationCode}`)),
    device.state === "Waiting" && h("button", { type: "button", class: "main", onclick: () => approve(device, update) }, t("devices.approve")),
    device.state !== "Blocked" && !isThis && h("button", { type: "button", onclick: () => block(device, update) }, t("devices.block")));
}

function approve(device, update) {
  const station = h("input", { maxlength: 10, autocomplete: "off", dir: "ltr" });
  openSheet(`${device.name}, ${shortCode(device.deviceId)}`, close => h("form", { onsubmit: action(async () => {
    await api.send("ApproveDevice", { deviceId: device.deviceId, stationCode: station.value.trim().toUpperCase() || null });
    close();
    await update();
  }, problem) }, field(t("devices.station"), station, t("devices.station-hint")), h("button", { class: "main" }, t("devices.approve"))));
}

function block(device, update) {
  const reason = h("input", { required: true, maxlength: 200 });
  openSheet(`${t("devices.block")}: ${device.name}`, close => h("form", { onsubmit: action(async () => {
    await api.send("BlockDevice", { deviceId: device.deviceId, reason: reason.value.trim() });
    close();
    await update();
  }, problem) }, field(t("devices.reason"), reason), h("button", { class: "danger" }, t("devices.block"))));
}

function person(user) {
  return h("div", { class: "row" }, h("div", {}, h("strong", {}, user.name), h("small", {}, t(`role.${user.role}`))),
    h("button", { type: "button", onclick: () => {
      const pin = h("input", { required: true, inputmode: "numeric", pattern: "[0-9]{4,8}", maxlength: 8, autocomplete: "off", dir: "ltr" });
      openSheet(user.name, close => h("form", { onsubmit: action(async () => {
        await api.send("SetPin", { userId: user.userId, pin: pin.value });
        close();
        say(t("saved"));
      }, problem) }, field(t("staff.new-pin"), pin, t("staff.pin-hint")), h("button", { class: "main" }, t("save"))));
    } }, t("staff.new-pin")));
}
