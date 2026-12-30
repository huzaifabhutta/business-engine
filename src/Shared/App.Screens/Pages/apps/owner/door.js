// Joining with a link, signing in, and opening a business as support.

import * as api from "../../shared/api.js";
import { action, field, h, say, show } from "../../shared/dom.js";
import { languageButton } from "../../shared/language.js";
import { currentLanguage, explain, speak, t } from "../../shared/words.js";

const problem = error => say(explain(error), "bad");
const secretInput = autocomplete => h("input", { type: "password", required: true, maxlength: 200, autocomplete, dir: "ltr" });
const stepInput = () => h("input", { required: true, inputmode: "numeric", pattern: "[0-9]{6}", maxlength: 6, autocomplete: "one-time-code", dir: "ltr" });
const nameInput = () => h("input", { required: true, maxlength: 100, autocomplete: "username", autocapitalize: "none", spellcheck: "false", dir: "ltr" });

export function enter(app, whenReady) {
  // Kept outside the page, so that another language does not ask for the invitation again.
  let invitation = null;
  const signInInstead = () => h("button", { type: "button", class: "quiet", onclick: () => goTo("#/") }, t("owner.sign-in"));
  open();

  function open() {
    const [name, ...rest] = location.hash.slice(2).split("/");
    if (name === "join") return join(rest).catch(error => frame(h("h1", {}, explain(error)), signInInstead()));
    return name === "support" ? support() : signIn();
  }

  function frame(...content) {
    show(app, h("main", { class: "start" }, h("div", { class: "start-card" }, content, languageButton(open))));
  }

  // The link works only once, so it does not stay in the history of the browser.
  function goTo(hash) {
    history.replaceState(null, "", hash);
    open();
  }

  function done(answer, isVisitor = false) {
    api.enter(answer, isVisitor);
    history.replaceState(null, "", "#/");
    whenReady();
  }

  async function join([businessId, siteId, userId, code]) {
    if (!invitation) {
      invitation = await api.ask("ReadInvitation", { businessId, siteId, userId, code });
      if (!api.recall("language")) speak(invitation.language);
    }
    const [name, password, secondStep] = [nameInput(), secretInput("new-password"), stepInput()];
    const label = encodeURIComponent(`${invitation.businessName}: ${invitation.name}`);
    const appLink = `otpauth://totp/${label}?secret=${invitation.secret}&issuer=${encodeURIComponent(invitation.businessName)}`;
    frame(h("p", { class: "place" }, invitation.businessName), h("h1", {}, t("join.title", { name: invitation.name })),
      h("form", { onsubmit: action(async () => {
        const answer = await api.send("Join", { businessId, siteId, userId, code, signInName: name.value.trim(), password: password.value, secondStep: secondStep.value });
        if (answer.isSignedIn) return done(answer);
        // The answer was lost on the way and cannot be given twice, but the account is there.
        say(t("join.sign-in-now"));
        goTo("#/");
      }, problem) },
      h("ol", {},
        h("li", {}, field(t("owner.name"), name, t("join.name-hint"))),
        h("li", {}, field(t("owner.password"), password, t("join.password-hint"))),
        h("li", {}, h("div", { class: "fields" }, h("p", {}, t("join.app")), h("a", { class: "as-button", href: appLink }, t("join.open-app")),
          h("p", { class: "hint" }, t("join.by-hand")), h("p", { class: "secret" }, invitation.secret.match(/.{1,4}/g).join(" ")))),
        h("li", {}, field(t("owner.second-step"), secondStep, t("join.second-step-hint")))),
      h("button", { class: "main" }, t("join.go"))));
  }

  function signIn() {
    const [name, password, secondStep] = [nameInput(), secretInput("current-password"), stepInput()];
    const result = h("p", { class: "pin-result", role: "alert" });
    frame(h("h1", {}, t("owner.sign-in")),
      h("form", { onsubmit: action(async () => {
        result.textContent = "";
        const answer = await api.send("SignInWithPassword", { signInName: name.value.trim(), password: password.value, secondStep: secondStep.value });
        if (answer.isSignedIn) return done(answer);
        secondStep.value = "";
        result.textContent = t("owner.wrong");
      }, error => { result.textContent = explain(error); }) },
      field(t("owner.name"), name), field(t("owner.password"), password), field(t("owner.second-step"), secondStep), result,
      h("button", { class: "main" }, t("sign-in.go"))),
      h("p", { class: "hint" }, t("owner.lost")));
    name.focus();
  }

  // Only support knows this address: /#/support
  function support() {
    const [key, code] = [secretInput("off"), h("input", { required: true, maxlength: 20, autocomplete: "off", autocapitalize: "characters", dir: "ltr" })];
    const reason = h("input", { required: true, minlength: 5, maxlength: 200, autocomplete: "off" });
    frame(h("h1", {}, t("support.visit")),
      h("form", { onsubmit: action(async () => {
        const answer = await api.send("VisitAsSupport", { key: key.value, code: code.value, reason: reason.value.trim() });
        if (answer.isSignedIn) done(answer, true);
        else say(t("failed"), "bad");
      }, problem) },
      field(t("support.key"), key), field(t("support.code"), code), field(t("support.reason"), reason, t("support.reason-hint")),
      h("button", { class: "main" }, t("sign-in.go"))), signInInstead());
  }
}
