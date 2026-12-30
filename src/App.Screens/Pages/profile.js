// What the business says about itself on receipts, and its tax rates.

import * as api from "./api.js";
import { action, field, h, openSheet, say, show } from "./dom.js";
import { dayText } from "./parts.js";
import { explain, t } from "./words.js";

const problem = error => say(explain(error), "bad");
const keyOf = rate => `${rate.category} ${rate.paymentKind}`;

export function profilePage(whenChanged) {
  return {
    name: "profile",
    title: "profile",
    roles: ["Owner"],
    open(page) {
      const update = async () => {
        const profile = await api.ask("ReadSiteProfile");
        show(page,
          profile.isManagedOnline && h("p", { class: "hint" }, t("refused:settings.managed-in-cloud")),
          details(profile, whenChanged), rates(profile, update));
      };
      update().catch(problem);
    },
  };
}

function details(profile, whenChanged) {
  const isFixed = profile.isManagedOnline;
  const text = (name, attributes) => h("input", { value: profile[name] ?? "", autocomplete: "off", dir: "auto", disabled: isFixed, ...attributes });
  const inputs = {
    businessName: text("businessName", { required: true, maxlength: 60 }),
    siteName: text("siteName", { required: true, maxlength: 60 }),
    address: text("address", { required: true, maxlength: 120 }),
    taxRegistration: text("taxRegistration", { maxlength: 30, dir: "ltr" }),
    operatorDiscountPercent: text("operatorDiscountPercent", { value: Number(profile.operatorDiscountPercent), required: true, type: "number", min: 0, max: 100, step: "0.01", dir: "ltr" }),
  };
  const languages = [["en", "English"], ["ur", "اردو"]].map(([value, name]) =>
    ({ value, name, input: h("input", { type: "radio", name: "language", checked: value === profile.language, disabled: isFixed }) }));

  return h("section", {}, h("h1", {}, t("profile")), h("form", { class: "card profile", onsubmit: action(async () => {
    const values = Object.fromEntries(Object.entries(inputs).map(([name, input]) => [name, input.value.trim()]));
    await api.send("SaveSiteProfile", { ...values, taxRegistration: values.taxRegistration || null, language: languages.find(l => l.input.checked).value });
    say(t("profile.saved"));
    whenChanged();
  }, problem) },
  field(t("profile.business"), inputs.businessName), field(t("profile.branch"), inputs.siteName),
  field(t("profile.address"), inputs.address), field(t("profile.tax-number"), inputs.taxRegistration, t("profile.tax-number-hint")),
  field(t("profile.discount"), inputs.operatorDiscountPercent, t("profile.discount-hint")),
  h("fieldset", {}, h("legend", {}, t("profile.language")), h("div", { class: "segments" }, languages.map(l => h("label", {}, l.input, h("span", {}, l.name))))),
  h("p", { class: "hint" }, t("profile.code"), " ", h("strong", { dir: "ltr" }, profile.siteCode), ". ", t("profile.code-hint")),
  !isFixed && h("button", { class: "main" }, t("save"))));
}

// The newest one that has begun counts. Those after it are still to come.
function stateOf(rate, all, today) {
  if (rate.startsOn > today) return "coming";
  return all.find(r => keyOf(r) === keyOf(rate) && r.startsOn <= today) === rate ? "now" : "past";
}

const nameOf = (rate, all) => [
  new Set(all.map(r => r.category)).size > 1 && rate.category, t(rate.paymentKind ? `rates.${rate.paymentKind}` : "rates.all"),
].filter(Boolean).join(", ");

function rates(profile, update) {
  const all = profile.taxRates;
  return h("section", {}, h("h1", {}, t("rates")),
    h("div", { class: "rows" }, all.map(rate => {
      const state = stateOf(rate, all, profile.today);
      return h("div", { class: `row rate ${state}` },
        h("div", {}, h("strong", {}, nameOf(rate, all)), h("small", {}, t(`rates.${state}`), " · ", t("rates.from", { day: dayText(rate.startsOn) }), " · ",
          rate.confirmedBy ? t("rates.confirmed", { name: rate.confirmedBy }) : t("rates.unconfirmed"))),
        h("strong", { dir: "ltr" }, `${Number(rate.percent)}%`));
    })),
    !profile.isManagedOnline && h("div", { class: "actions" }, h("button", { type: "button", onclick: () => change(profile, update) }, t("rates.new"))));
}

function change(profile, update) {
  const all = profile.taxRates;
  const starts = h("input", { type: "date", required: true, min: profile.today, value: profile.today });
  const kinds = [...new Map(all.map(r => [keyOf(r), r])).values()].map(kind => {
    const known = all.filter(r => keyOf(r) === keyOf(kind));
    const now = known.find(r => r.startsOn <= profile.today) ?? known.at(-1);
    return { now, input: h("input", { type: "number", required: true, min: 0, max: 100, step: "0.01", value: Number(now.percent), dir: "ltr" }) };
  });
  const isConfirmed = h("input", { type: "checkbox", required: !profile.isTest });
  openSheet(t("rates.new"), close => h("form", { onsubmit: action(async () => {
    await api.send("ChangeTaxRates", {
      startsOn: starts.value, isConfirmed: isConfirmed.checked,
      rates: kinds.map(({ now, input }) => ({ category: now.category, paymentKind: now.paymentKind, percent: input.value })),
    });
    close();
    say(t("saved"));
    await update();
  }, problem) },
  field(t("rates.starts"), starts, t("rates.starts-hint")),
  kinds.map(({ now, input }) => field(`${nameOf(now, all)} (%)`, input)),
  h("label", { class: "check" }, isConfirmed, h("span", {}, t("rates.confirm"))),
  h("button", { class: "main" }, t("save"))));
}
