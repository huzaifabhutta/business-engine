import { type ReactNode, useEffect, useState } from "react";
import { Field, Form, SendButton } from "../shared/Form";
import { say } from "../shared/messages";
import { explain, speak } from "../shared/words";
import { type Answer, ask, hasLanguage, send, t } from "./connection";
import { type Done, NameInput, SecondStepInput } from "./Door";

interface JoinProps {
  /** The business, the branch, the person and the code of the link. */
  link: string[];
  whenDone: Done;

  /** The account is there, but the answer got lost. */
  whenLost: () => void;
  instead: ReactNode;
}

/** An owner opens the link of an invitation, and chooses how to sign in from now on. */
export function Join({ link: [businessId = "", siteId = "", userId = "", code = ""], whenDone, whenLost, instead }: JoinProps) {
  const [invitation, setInvitation] = useState<Answer<"ReadInvitation"> | null>(null);
  const [problem, setProblem] = useState<unknown>(null);
  useEffect(() => {
    let isWanted = true;
    ask("ReadInvitation", { businessId, siteId, userId, code }).then(found => {
      if (!isWanted) return;
      if (!hasLanguage()) speak(found.language);
      setInvitation(found);
    }, error => { if (isWanted) setProblem(error); });
    return () => { isWanted = false; };
  }, [businessId, siteId, userId, code]);
  if (problem) return <><h1>{explain(problem)}</h1>{instead}</>;
  if (!invitation) return null;

  const { businessName, name, secret } = invitation;
  const appLink = `otpauth://totp/${encodeURIComponent(`${businessName}: ${name}`)}?secret=${secret}&issuer=${encodeURIComponent(businessName)}`;
  return (
    <>
      <p className="place">{businessName}</p>
      <h1>{t("join.title", { name })}</h1>
      <Form onSend={async values => {
        const answer = await send("Join", {
          businessId, siteId, userId, code, signInName: values.text("name"), password: values.exact("password"), secondStep: values.exact("second-step"),
        });
        if (answer.isSignedIn) { whenDone(answer); return; }
        say(t("join.sign-in-now"));
        whenLost();
      }}>
        <ol>
          <li><Field label={t("owner.name")} hint={t("join.name-hint")}><NameInput /></Field></li>
          <li><Field label={t("owner.password")} hint={t("join.password-hint")}><input name="password" type="password" required maxLength={200} autoComplete="new-password" dir="ltr" /></Field></li>
          <li>
            <div className="fields">
              <p>{t("join.app")}</p>
              <a className="as-button" href={appLink}>{t("join.open-app")}</a>
              <p className="hint">{t("join.by-hand")}</p>
              <p className="secret">{secret.match(/.{1,4}/g)?.join(" ")}</p>
            </div>
          </li>
          <li><Field label={t("owner.second-step")} hint={t("join.second-step-hint")}><SecondStepInput /></Field></li>
        </ol>
        <SendButton>{t("join.go")}</SendButton>
      </Form>
    </>
  );
}
