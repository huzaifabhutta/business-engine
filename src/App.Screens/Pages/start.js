// From an unknown device to a person who is signed in.

import * as api from "./api.js";
import { action, field, h, say, show } from "./dom.js";
import { keypad } from "./keypad.js";
import { avatar, dateAndTime } from "./parts.js";
import { currentLanguage, explain, speak, t } from "./words.js";

const problem = error => say(explain(error), "bad");

// Compared by eye, so that a manager approves the right device and not that of a stranger.
export const shortCode = deviceId => deviceId.slice(-4).toUpperCase();

export async function start(app, whenReady) {
  let timer = 0;
  let isForSupport = false;
  await next();

  async function next() {
    clearTimeout(timer);
    try {
      if (!await api.findSite()) return frame(h("h1", {}, t("connect.no-site")), later(5000));
      const site = await api.readSite(currentLanguage());
      speak(currentLanguage(), site.labels);
      document.title = site.businessName;
      return api.person()?.code ? whenReady(site) : chooseName(site);
    } catch (error) {
      if (error.code === "device.not-recognised") return askForApproval();
      if (error.code === "device.not-approved") return waitForApproval();
      if (error.code === api.damaged) return showDamage(error.details);
      if (error.code === "device.blocked") return frame(h("h1", {}, t("connect.blocked")), later(30000));
      frame(h("h1", {}, error.code ? explain(error) : t("offline")), later(3000));
    }
  }

  function later(milliseconds) { timer = setTimeout(next, milliseconds); }

  function frame(...content) {
    show(app, h("main", { class: "start" }, h("div", { class: "start-card" }, content, languageButton(next))));
  }

  function askForApproval() {
    const name = h("input", { required: true, maxlength: 40, placeholder: t("connect.example"), autocomplete: "off" });
    frame(h("h1", {}, t("connect.title")), h("p", {}, t("connect.explain")),
      h("form", { onsubmit: action(async () => { await api.introduce(name.value.trim()); await next(); }, problem) },
        field(t("connect.name"), name), h("button", { class: "main" }, t("connect.ask"))));
    name.focus();
  }

  function waitForApproval() {
    frame(h("h1", {}, t("connect.waiting")), h("p", {}, t("connect.waiting-explain")),
      h("p", { class: "device-code" }, shortCode(api.device().deviceId)), later(2000));
  }

  function showDamage({ details, newestBackup, backupFile, hasOnlineCopy, program }) {
    frame(h("h1", {}, t("damage.title")),
      h("ol", { class: "steps" }, ["damage.keep", "damage.paper", "damage.call"].map(step => h("li", {}, t(step)))),
      h("dl", {},
        h("dt", {}, t("damage.backup")), h("dd", {}, newestBackup ? h("bdi", {}, dateAndTime(newestBackup)) : t("copy.never")),
        h("dt", {}, t("copy")), h("dd", {}, t(hasOnlineCopy ? "yes" : "no"))),
      // This page is made anew every few seconds, also while someone reads it out.
      h("details", { open: isForSupport, ontoggle: event => { isForSupport = event.target.open; } }, h("summary", {}, t("damage.support")),
        h("p", { class: "code", dir: "ltr" }, details), backupFile && h("p", { class: "code", dir: "ltr" }, `${program} --restore "${backupFile}"`),
        hasOnlineCopy && h("p", { class: "code", dir: "ltr" }, `${program} --replace`)),
      later(5000));
  }

  // Someone who was added a moment ago finds their name here, and someone who was removed is gone.
  async function lookForOthers(site) {
    const mine = timer;
    try {
      const now = await api.readSite(currentLanguage());
      if (timer !== mine) return;
      if (JSON.stringify(now.staff) !== JSON.stringify(site.staff)) return chooseName(now);
    } catch {
      if (timer === mine) await next();
      return;
    }
    timer = setTimeout(() => lookForOthers(site), 3000);
  }

  function chooseName(site) {
    clearTimeout(timer);
    timer = setTimeout(() => lookForOthers(site), 3000);
    frame(h("p", { class: "place" }, `${site.businessName}, ${site.siteName}`), h("h1", {}, t("sign-in.who")),
      h("div", { class: "people" }, site.staff.map(user => h("button", { type: "button", onclick: () => enterPin(site, user) },
        avatar(user.name), h("strong", {}, user.name), h("small", {}, t(`role.${user.role}`))))));
    app.querySelector(".start-card").classList.add("wide");
  }

  function enterPin(site, user) {
    clearTimeout(timer);
    timer = 0;
    const pin = h("input", { type: "password", inputmode: "none", autocomplete: "off", maxlength: 8, "aria-label": t("sign-in.pin"), class: "pin" });
    const result = h("p", { class: "pin-result", role: "alert" });
    const go = action(async () => {
      result.textContent = "";
      const answer = await api.signIn(user, pin.value);
      pin.value = "";
      if (answer.status === "SignedIn") return whenReady(site);
      const time = answer.until && new Date(answer.until).toLocaleTimeString("en-PK", { hour: "numeric", minute: "2-digit" });
      result.textContent = answer.status === "Locked" ? t("sign-in.locked", { time }) : t("sign-in.wrong");
      pin.focus();
    }, error => { pin.value = ""; result.textContent = explain(error); });

    frame(h("div", { class: "start-person" }, avatar(user.name), h("h1", {}, user.name)),
      h("form", { onsubmit: go }, pin, result,
        keypad(pin, 8, h("button", { class: "main" }, "✓"))),
      h("button", { type: "button", class: "quiet", onclick: () => chooseName(site) }, t("sign-in.back")));
    pin.focus();
  }
}

export function languageButton(after) {
  return h("button", { type: "button", class: "quiet language", onclick: () => {
    speak(currentLanguage() === "ur" ? "en" : "ur");
    api.keep("language", currentLanguage());
    after();
  } }, t("language"));
}

