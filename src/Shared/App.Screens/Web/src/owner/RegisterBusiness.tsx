import { type ReactNode, useState } from "react";
import { readKinds } from "../../../Pages/shared/applications.js";
import { Field, Form, SendButton } from "../shared/Form";
import { useAnswer } from "../shared/useAnswer";
import { hasLanguage, send, t } from "./connection";

const Areas = ["PRA", "SRB", "KPRA", "BRA", "FBR"] as const;

/** A new business registers itself with its first branch. The owner then chooses a password, as after every invitation. */
export function RegisterBusiness({ instead }: { instead: ReactNode }) {
  // The page stays in the language of the person, whatever the receipts are in.
  const [language] = useState(() => document.documentElement.lang === "ur" && hasLanguage() ? "ur" : "en");
  const [kinds] = useAnswer(readKinds);
  if (!kinds) return null;
  return (
    <>
      <h1>{t("register")}</h1>
      <p className="hint">{t("register.explain")}</p>
      <Form onSend={async values => {
        const { link } = await send("Register", {
          businessName: values.text("business"), siteName: values.text("branch") || null, siteCode: values.text("code"), address: values.text("address"),
          area: values.exact("area"), ownerName: values.text("owner"), language: values.exact("language"),
          kind: kinds.length > 1 ? values.exact("kind") : null,
        });

        // The link works only once, so it does not stay in the history of the browser.
        location.replace(link.slice(link.indexOf("#")));
      }}>
        {kinds.length > 1 && (
          <Field label={t("register.kind")}>
            <select name="kind" required defaultValue="">
              <option value="" disabled>{t("register.kind-select")}</option>
              {kinds.map(({ name, title }) => <option key={name} value={name}>{title[document.documentElement.lang === "ur" ? 1 : 0]}</option>)}
            </select>
          </Field>
        )}
        <Field label={t("profile.business")}><input name="business" required maxLength={60} autoComplete="organization" autoFocus /></Field>
        <Field label={t("profile.branch")} hint={t("register.branch-hint")}><input name="branch" maxLength={60} autoComplete="off" /></Field>
        <Field label={t("profile.address")}><input name="address" required maxLength={120} autoComplete="street-address" /></Field>
        <Field label={t("register.area")}>
          <select name="area" required defaultValue="PRA">{Areas.map(area => <option key={area} value={area}>{t(`area.${area}`)}</option>)}</select>
        </Field>
        <Field label={t("register.code")} hint={t("register.code-hint")}>
          <input name="code" required maxLength={10} pattern="[A-Za-z0-9]{1,10}" defaultValue="A" autoComplete="off" autoCapitalize="characters" spellCheck={false} dir="ltr" />
        </Field>
        <Field label={t("profile.language")}>
          <select name="language" defaultValue={language}><option value="en">English</option><option value="ur">اردو</option></select>
        </Field>
        <Field label={t("register.owner")}><input name="owner" required maxLength={60} autoComplete="name" /></Field>
        <SendButton>{t("register.go")}</SendButton>
      </Form>
      {instead}
    </>
  );
}
