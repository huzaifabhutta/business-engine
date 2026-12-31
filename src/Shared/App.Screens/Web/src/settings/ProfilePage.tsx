// What the business says about itself on receipts, and its tax rates.

import { useState } from "react";
import { type Answer, ask, send } from "../shared/engine";
import { Check, Choice, Field, Form, SendButton } from "../shared/Form";
import { say } from "../shared/messages";
import { Sheet } from "../shared/Sheet";
import { dayText } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { t } from "../shared/words";
import { elsewhereText, isChangedElsewhere } from "./managed";
import { ReceiptLook } from "./ReceiptLook";

type Profile = Answer<"ReadSiteProfile">;
type Rate = Profile["taxRates"][number];

export function ProfilePage({ whenChanged }: { whenChanged: () => void }) {
  const [profile, readAgain] = useAnswer(() => ask("ReadSiteProfile"));
  if (!profile) return null;
  return (
    <>
      {isChangedElsewhere(profile) && <p className="hint">{elsewhereText()}</p>}
      <Details profile={profile} whenChanged={whenChanged} />
      <ReceiptLook isFixed={isChangedElsewhere(profile)} />
      <Rates profile={profile} whenChanged={readAgain} />
    </>
  );
}

function Details({ profile, whenChanged }: { profile: Profile; whenChanged: () => void }) {
  const isFixed = isChangedElsewhere(profile);
  const text = { autoComplete: "off", dir: "auto", disabled: isFixed };
  return (
    <section>
      <h1>{t("profile")}</h1>
      <Form className="card profile" onSend={async values => {
        await send("SaveSiteProfile", {
          businessName: values.text("businessName"), siteName: values.text("siteName"), address: values.text("address"),
          taxRegistration: values.text("taxRegistration") || null, language: values.text("language"), operatorDiscountPercent: values.text("discount"),
        });
        say(t("profile.saved"));
        whenChanged();
      }}>
        <Field label={t("profile.business")}><input {...text} name="businessName" defaultValue={profile.businessName} required maxLength={60} /></Field>
        <Field label={t("profile.branch")}><input {...text} name="siteName" defaultValue={profile.siteName} required maxLength={60} /></Field>
        <Field label={t("profile.address")}><input {...text} name="address" defaultValue={profile.address} required maxLength={120} /></Field>
        <Field label={t("profile.tax-number")} hint={t("profile.tax-number-hint")}>
          <input {...text} name="taxRegistration" defaultValue={profile.taxRegistration ?? ""} maxLength={30} dir="ltr" />
        </Field>
        <Field label={t("profile.discount")} hint={t("profile.discount-hint")}>
          <input {...text} name="discount" defaultValue={Number(profile.operatorDiscountPercent)} required type="number" min={0} max={100} step="0.01" dir="ltr" />
        </Field>
        <Choice name="language" label={t("profile.language")} chosen={profile.language} isFixed={isFixed}
          options={[{ value: "en", words: "English" }, { value: "ur", words: "اردو" }]} />
        <p className="hint">{t("profile.code")} <strong dir="ltr">{profile.siteCode}</strong>. {t("profile.code-hint")}</p>
        {!isFixed && <SendButton>{t("save")}</SendButton>}
      </Form>
    </section>
  );
}

const keyOf = (rate: Rate) => `${rate.category} ${rate.paymentKind}`;

// The newest one that has begun counts. Those after it are still to come.
function stateOf(rate: Rate, { taxRates, today }: Profile) {
  if (rate.startsOn > today) return "coming";
  return taxRates.find(r => keyOf(r) === keyOf(rate) && r.startsOn <= today) === rate ? "now" : "past";
}

function kindOf(rate: Rate) {
  if (rate.paymentKind === null) return t("rates.all");
  return t(rate.paymentKind === "Cash" ? "rates.Cash" : "rates.Digital");
}

function nameOf(rate: Rate, all: Rate[]) {
  const hasCategories = new Set(all.map(r => r.category)).size > 1;
  return hasCategories ? `${rate.category}, ${kindOf(rate)}` : kindOf(rate);
}

function Rates({ profile, whenChanged }: { profile: Profile; whenChanged: () => Promise<void> }) {
  const [isChanging, setChanging] = useState(false);
  const all = profile.taxRates;
  return (
    <section>
      <h1>{t("rates")}</h1>
      <div className="rows">
        {all.map(rate => {
          const state = stateOf(rate, profile);
          return (
            <div key={`${keyOf(rate)} ${rate.startsOn}`} className={`row rate ${state}`}>
              <div>
                <strong>{nameOf(rate, all)}</strong>
                <small>{t(`rates.${state}`)} · {t("rates.from", { day: dayText(rate.startsOn) })} · {rate.confirmedBy ? t("rates.confirmed", { name: rate.confirmedBy }) : t("rates.unconfirmed")}</small>
              </div>
              <strong dir="ltr">{Number(rate.percent)}%</strong>
            </div>
          );
        })}
      </div>
      {!isChangedElsewhere(profile) && <div className="actions"><button type="button" onClick={() => setChanging(true)}>{t("rates.new")}</button></div>}
      {isChanging && <NewRates profile={profile} onClose={() => setChanging(false)} whenChanged={whenChanged} />}
    </section>
  );
}

function NewRates({ profile, onClose, whenChanged }: { profile: Profile; onClose: () => void; whenChanged: () => Promise<void> }) {
  const all = profile.taxRates;

  // One field for each kind, with the rate of today in it.
  const kinds = [...new Set(all.map(keyOf))].flatMap(key => {
    const known = all.filter(r => keyOf(r) === key);
    return known.find(r => r.startsOn <= profile.today) ?? known.at(-1) ?? [];
  });
  return (
    <Sheet title={t("rates.new")} onClose={onClose}>
      <Form onSend={async values => {
        await send("ChangeTaxRates", {
          startsOn: values.text("startsOn"), isConfirmed: values.isOn("isConfirmed"),
          rates: kinds.map(kind => ({ category: kind.category, paymentKind: kind.paymentKind, percent: values.text(keyOf(kind)) })),
        });
        onClose();
        say(t("saved"));
        await whenChanged();
      }}>
        <Field label={t("rates.starts")} hint={t("rates.starts-hint")}><input name="startsOn" type="date" required min={profile.today} defaultValue={profile.today} /></Field>
        {kinds.map(kind => (
          <Field key={keyOf(kind)} label={`${nameOf(kind, all)} (%)`}>
            <input name={keyOf(kind)} type="number" required min={0} max={100} step="0.01" defaultValue={Number(kind.percent)} dir="ltr" />
          </Field>
        ))}
        <Check name="isConfirmed" required={!profile.isTest}>{t("rates.confirm")}</Check>
        <SendButton>{t("save")}</SendButton>
      </Form>
    </Sheet>
  );
}
