// From an unknown device to a person who is signed in.

import * as api from "./api.js";
import { action, field, h, say, show } from "./dom.js";
import { currentLanguage, explain, speak, t } from "./words.js";

const problem = error => say(explain(error), "bad");

// Compared by eye, so that a manager approves the right device and not that of a stranger.
export const shortCode = deviceId => deviceId.slice(-4).toUpperCase();

export async function start(app, whenReady) {
  let timer = 0;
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

  function chooseName(site) {
    frame(h("p", { class: "place" }, `${site.businessName}, ${site.siteName}`), h("h1", {}, t("sign-in.who")),
      h("div", { class: "people" }, site.staff.map(user => h("button", { type: "button", onclick: () => enterPin(site, user) },
        h("strong", {}, user.name), h("span", {}, t(`role.${user.role}`))))));
  }

  function enterPin(site, user) {
    const pin = h("input", { type: "password", inputmode: "none", autocomplete: "off", maxlength: 8, "aria-label": t("sign-in.pin"), class: "pin" });
    const result = h("p", { class: "pin-result", role: "alert" });
    const key = digit => h("button", { type: "button", onclick: () => { if (pin.value.length < 8) pin.value += digit; } }, digit);
    const go = action(async () => {
      result.textContent = "";
      const answer = await api.signIn(user, pin.value);
      pin.value = "";
      if (answer.status === "SignedIn") return whenReady(site);
      const time = answer.until && new Date(answer.until).toLocaleTimeString("en-PK", { hour: "numeric", minute: "2-digit" });
      result.textContent = answer.status === "Locked" ? t("sign-in.locked", { time }) : t("sign-in.wrong");
      pin.focus();
    }, error => { pin.value = ""; result.textContent = explain(error); });

    frame(h("h1", {}, user.name),
      h("form", { onsubmit: go }, pin, result,
        h("div", { class: "keys", dir: "ltr" }, ["1", "2", "3", "4", "5", "6", "7", "8", "9"].map(key),
          h("button", { type: "button", "aria-label": t("remove"), onclick: () => { pin.value = pin.value.slice(0, -1); } }, "⌫"), key("0"),
          h("button", { class: "main" }, "✓"))),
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

